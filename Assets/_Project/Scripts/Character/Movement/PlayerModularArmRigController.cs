using ScrapCircuit.Circuit;
using ScrapCircuit.Core;
using UnityEngine;

namespace ScrapCircuit.Character
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(20)]
    [RequireComponent(typeof(ChassisSocketSystem))]
    public sealed class PlayerModularArmRigController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Animator animator;
        [SerializeField] private ChassisSocketSystem socketSystem;
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private Transform visualRoot;

        [Header("Elbow Mount Alignment")]
        [SerializeField] private float elbowTuckOffsetMeters = -0.04f;
        [SerializeField] private float leftArmRollDegrees = 90f;
        [SerializeField] private float rightArmRollDegrees = -90f;
        [SerializeField] private bool mirrorLeftArmX = true;
        [SerializeField] private bool mirrorRightArmX = false;

        [Header("Firing Arm Aim")]
        [SerializeField, Min(0.02f)] private float aimRaiseDuration = 0.11f;
        [SerializeField, Min(0.02f)] private float aimLowerDuration = 0.18f;
        [SerializeField, Min(0f)] private float aimHoldAfterFireSeconds = 0.35f;
        [SerializeField, Range(0.8f, 1f)] private float aimReadyThreshold = 0.98f;
        [SerializeField, Range(15f, 85f)] private float maxFireYawFromChestDegrees = 55f;
        [SerializeField, Range(-0.35f, 0.35f)] private float upperArmAimPitchBias = -0.10f;

        [Header("Ready Carry Stance (Torch)")]
        [SerializeField, Range(-35f, 0f)] private float readyCarryPitchDegrees = -15f;
        [SerializeField, Range(-0.15f, 0.45f)] private float bentElbowIdleForward = 0.08f;
        [SerializeField, Range(-0.15f, 0.45f)] private float bentElbowFireForward = 0.18f;
        [SerializeField, Range(0f, 0.45f)] private float bentElbowOutwardClearance = 0.22f;
        [SerializeField, Min(0.02f)] private float readyCarryBlendDuration = 0.16f;
        [SerializeField, Min(0.015f)] private float readyFireRaiseDuration = 0.045f;
        [SerializeField, Min(0.02f)] private float readyFireLowerDuration = 0.12f;
        [SerializeField, Min(0f)] private float readyFireHoldSeconds = 0.25f;
        [SerializeField, Min(0.1f)] private float carryWalkReferenceSpeed = 4.2f;
        [SerializeField, Min(1f)] private float carryWalkFrequency = 7.5f;
        [SerializeField, Range(0f, 10f)] private float carryWalkPitchAmplitude = 3.2f;
        [SerializeField, Range(0f, 12f)] private float carryWalkYawAmplitude = 4.5f;

        private IAimProvider _aimProvider;
        private Transform _leftUpperArm;
        private Transform _leftLowerArm;
        private Transform _leftHand;
        private Transform _rightUpperArm;
        private Transform _rightLowerArm;
        private Transform _rightHand;
        private Transform _leftElbowMount;
        private Transform _rightElbowMount;
        private float _leftCarryProgress;
        private float _rightCarryProgress;
        private float _leftAimProgress;
        private float _rightAimProgress;
        private float _leftAimHoldTimer;
        private float _rightAimHoldTimer;
        private float _carryWalkPhase;
        private bool _isBound;
        private bool _isSubscribed;

        public Transform LeftElbowMount => _leftElbowMount;
        public Transform RightElbowMount => _rightElbowMount;
        public float LeftAimProgress => _leftAimProgress;
        public float RightAimProgress => _rightAimProgress;
        public float LeftCarryProgress => _leftCarryProgress;
        public float RightCarryProgress => _rightCarryProgress;

        private void Awake()
        {
            ResolveReferences();
        }

        private void OnEnable()
        {
            ResolveReferences();
            SubscribeSocketEvents();
        }

        private void OnDisable()
        {
            UnsubscribeSocketEvents();
        }

        private void Start()
        {
            BindBoneSocketsIfNeeded();
            SyncEquippedArmReadiness();
        }

        private void LateUpdate()
        {
            if (!_isBound)
            {
                BindBoneSocketsIfNeeded();
            }

            if (socketSystem == null || animator == null || !animator.isActiveAndEnabled)
            {
                return;
            }

            float dt = Time.deltaTime;
            bool leftHasReadyCarry = HasReadyCarryInSocket(ChassisSocketType.LeftArm);
            bool rightHasReadyCarry = HasReadyCarryInSocket(ChassisSocketType.RightArm);
            float carryStep = dt / Mathf.Max(0.01f, readyCarryBlendDuration);
            _leftCarryProgress = Mathf.MoveTowards(_leftCarryProgress, leftHasReadyCarry ? 1f : 0f, carryStep);
            _rightCarryProgress = Mathf.MoveTowards(_rightCarryProgress, rightHasReadyCarry ? 1f : 0f, carryStep);

            bool leftFiring = socketSystem.IsLeftChannelFiring && _leftElbowMount != null && _leftElbowMount.childCount > 0;
            bool rightFiring = socketSystem.IsRightChannelFiring && _rightElbowMount != null && _rightElbowMount.childCount > 0;
            bool leftInReady = leftHasReadyCarry && _leftCarryProgress >= 0.85f;
            bool rightInReady = rightHasReadyCarry && _rightCarryProgress >= 0.85f;

            _leftAimProgress = StepAimProgress(
                _leftAimProgress,
                leftFiring,
                ref _leftAimHoldTimer,
                dt,
                leftInReady ? readyFireRaiseDuration : aimRaiseDuration,
                leftInReady ? readyFireLowerDuration : aimLowerDuration,
                leftInReady ? readyFireHoldSeconds : aimHoldAfterFireSeconds);

            _rightAimProgress = StepAimProgress(
                _rightAimProgress,
                rightFiring,
                ref _rightAimHoldTimer,
                dt,
                rightInReady ? readyFireRaiseDuration : aimRaiseDuration,
                rightInReady ? readyFireLowerDuration : aimLowerDuration,
                rightInReady ? readyFireHoldSeconds : aimHoldAfterFireSeconds);

            SyncEquippedArmReadiness();

            float moveFactor = ResolveLocomotionFactor(dt);
            if (_leftAimProgress <= 0.001f && _rightAimProgress <= 0.001f &&
                _leftCarryProgress <= 0.001f && _rightCarryProgress <= 0.001f)
            {
                return;
            }

            Vector3 chestForward = ResolveChestForward();
            Vector3 fireAimDir = PlayerArmRigMath.ClampFlatDirectionToCone(
                ResolveFlatAimDirection(),
                chestForward,
                maxFireYawFromChestDegrees);

            ApplyArmStance(_leftUpperArm, _leftLowerArm, _leftElbowMount, chestForward, fireAimDir, _leftCarryProgress, _leftAimProgress, moveFactor, 0f, -1f);
            ApplyArmStance(_rightUpperArm, _rightLowerArm, _rightElbowMount, chestForward, fireAimDir, _rightCarryProgress, _rightAimProgress, moveFactor, Mathf.PI, 1f);
        }

        public static Vector3 ComputeReadyCarryDirection(
            Vector3 flatAimDir,
            float pitchDegrees,
            float walkPhase,
            float moveFactor,
            float pitchAmplitude,
            float yawAmplitude,
            float armPhaseOffset) =>
            PlayerArmRigMath.ComputeReadyCarryDirection(flatAimDir, pitchDegrees, walkPhase, moveFactor, pitchAmplitude, yawAmplitude, armPhaseOffset);

        public static float StepAimProgress(
            float currentProgress,
            bool isFiring,
            ref float holdTimer,
            float dt,
            float raiseDuration,
            float lowerDuration,
            float holdAfterFireSeconds) =>
            PlayerArmRigMath.StepAimProgress(currentProgress, isFiring, ref holdTimer, dt, raiseDuration, lowerDuration, holdAfterFireSeconds);

        public static bool IsAimProgressReady(float progress, float threshold) =>
            PlayerArmRigMath.IsAimProgressReady(progress, threshold);

        private void SubscribeSocketEvents()
        {
            if (_isSubscribed || socketSystem == null) return;
            socketSystem.ModuleEquipped += HandleModuleEquipped;
            _isSubscribed = true;
        }

        private void UnsubscribeSocketEvents()
        {
            if (!_isSubscribed || socketSystem == null) return;
            socketSystem.ModuleEquipped -= HandleModuleEquipped;
            _isSubscribed = false;
        }

        private void HandleModuleEquipped(int socketIndex, ModuleDefinition definition) => SyncEquippedArmReadiness();

        private void SyncEquippedArmReadiness()
        {
            if (socketSystem == null || !_isBound)
            {
                return;
            }

            bool leftReady = IsAimProgressReady(_leftAimProgress, aimReadyThreshold);
            bool rightReady = IsAimProgressReady(_rightAimProgress, aimReadyThreshold);

            int count = socketSystem.SocketCount;
            for (int i = 0; i < count; i++)
            {
                WeaponModuleBase mod = socketSystem.GetEquippedModule(i);
                if (mod == null)
                {
                    continue;
                }

                ChassisSocketType type = socketSystem.GetSocketType(i);
                if (type == ChassisSocketType.LeftArm)
                {
                    mod.SetAimPoseReady(_leftElbowMount == null || leftReady);
                }
                else if (type == ChassisSocketType.RightArm)
                {
                    mod.SetAimPoseReady(_rightElbowMount == null || rightReady);
                }
            }
        }

        public void BindBoneSocketsIfNeeded()
        {
            if (_isBound)
            {
                return;
            }

            ResolveReferences();
            if (animator == null || !animator.isHuman || socketSystem == null)
            {
                return;
            }

            _leftUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            _leftLowerArm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            _leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            _rightUpperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            _rightLowerArm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            _rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);

            if (_leftLowerArm != null)
            {
                _leftElbowMount = EnsureElbowMount(_leftLowerArm, _leftHand, "ElbowMount_Left", leftArmRollDegrees, mirrorX: mirrorLeftArmX);
                socketSystem.SetSocketTransformOverride(ChassisSocketType.LeftArm, _leftElbowMount);
            }

            if (_rightLowerArm != null)
            {
                _rightElbowMount = EnsureElbowMount(_rightLowerArm, _rightHand, "ElbowMount_Right", rightArmRollDegrees, mirrorX: mirrorRightArmX);
                socketSystem.SetSocketTransformOverride(ChassisSocketType.RightArm, _rightElbowMount);
            }

            _isBound = _leftElbowMount != null || _rightElbowMount != null;
            SyncEquippedArmReadiness();
        }

        public static Vector3 ComputeInverseLossyScale(Vector3 lossyScale) =>
            PlayerArmRigMath.ComputeInverseLossyScale(lossyScale);

        public static Vector3 ComputeMountLocalScale(Vector3 boneLossyScale, bool mirrorX) =>
            PlayerArmRigMath.ComputeMountLocalScale(boneLossyScale, mirrorX);

        private void ResolveReferences()
        {
            if (socketSystem == null) socketSystem = GetComponent<ChassisSocketSystem>();
            if (motor == null) motor = GetComponent<PlayerMotor>();
            if (_aimProvider == null) _aimProvider = GetComponent<IAimProvider>();
            if (visualRoot == null)
            {
                Transform found = transform.Find("VisualRoot");
                visualRoot = found != null ? found : transform;
            }
            if (animator == null) animator = GetComponentInChildren<Animator>(true);
        }

        private Transform EnsureElbowMount(Transform lowerArmBone, Transform handBone, string mountName, float rollDegrees, bool mirrorX)
        {
            Transform existing = lowerArmBone.Find(mountName);
            Transform mount = existing != null ? existing : new GameObject(mountName).transform;
            mount.SetParent(lowerArmBone, false);

            Vector3 forearmDirLocal = (handBone != null && handBone.parent == lowerArmBone && handBone.localPosition.sqrMagnitude > 1e-10f)
                ? handBone.localPosition.normalized
                : Vector3.up;

            Vector3 refWorldUp = visualRoot != null ? visualRoot.forward : transform.forward;
            Vector3 refLocalUp = lowerArmBone.InverseTransformDirection(refWorldUp);
            Vector3 orthoUp = Vector3.ProjectOnPlane(refLocalUp, forearmDirLocal);
            if (orthoUp.sqrMagnitude < 1e-6f)
            {
                orthoUp = Vector3.ProjectOnPlane(Vector3.forward, forearmDirLocal);
                if (orthoUp.sqrMagnitude < 1e-6f)
                {
                    orthoUp = Vector3.right;
                }
            }

            Quaternion baseRot = Quaternion.LookRotation(forearmDirLocal, orthoUp.normalized);
            mount.localRotation = Mathf.Abs(rollDegrees) > 0.01f
                ? baseRot * Quaternion.AngleAxis(rollDegrees, Vector3.forward)
                : baseRot;

            Vector3 invScale = ComputeInverseLossyScale(lowerArmBone.lossyScale);
            mount.localScale = ComputeMountLocalScale(lowerArmBone.lossyScale, mirrorX);
            mount.localPosition = forearmDirLocal * (elbowTuckOffsetMeters * invScale.y);
            return mount;
        }

        private Vector3 ResolveChestForward()
        {
            Vector3 fallback = animator != null
                ? animator.transform.forward
                : (visualRoot != null ? visualRoot.forward : transform.forward);

            if (_leftUpperArm != null && _rightUpperArm != null)
            {
                return PlayerArmRigMath.ComputeChestForward(_leftUpperArm.position, _rightUpperArm.position, fallback);
            }

            fallback.y = 0f;
            return fallback.sqrMagnitude > 0.0001f ? fallback.normalized : transform.forward;
        }

        private Vector3 ResolveFlatAimDirection()
        {
            Vector3 dir = (_aimProvider != null && _aimProvider.HasValidAim)
                ? _aimProvider.AimDirection
                : (visualRoot != null ? visualRoot.forward : transform.forward);
            dir.y = 0f;
            return dir.sqrMagnitude > 0.0001f ? dir.normalized : transform.forward;
        }

        private bool HasReadyCarryInSocket(ChassisSocketType socketType)
        {
            if (socketSystem == null) return false;
            int count = socketSystem.SocketCount;
            for (int i = 0; i < count; i++)
            {
                if (socketSystem.GetSocketType(i) != socketType) continue;
                WeaponModuleBase mod = socketSystem.GetEquippedModule(i);
                return mod != null && mod.HasReadyCarryStance;
            }
            return false;
        }

        private float ResolveLocomotionFactor(float dt)
        {
            if (motor == null)
            {
                return 0f;
            }

            Vector3 vel = motor.PlanarVelocity;
            vel.y = 0f;
            float moveFactor = Mathf.Clamp01(vel.magnitude / Mathf.Max(0.1f, carryWalkReferenceSpeed));
            if (moveFactor > 0.05f)
            {
                _carryWalkPhase += dt * carryWalkFrequency * (0.55f + 0.45f * moveFactor);
                if (_carryWalkPhase > Mathf.PI * 200f)
                {
                    _carryWalkPhase -= Mathf.PI * 200f;
                }
            }

            return moveFactor;
        }

        private void ApplyArmStance(
            Transform upperArm,
            Transform lowerArm,
            Transform elbowMount,
            Vector3 chestForward,
            Vector3 fireAimDir,
            float carryProgress,
            float aimProgress,
            float moveFactor,
            float armPhaseOffset,
            float sideSign)
        {
            if (carryProgress <= 0.001f && aimProgress <= 0.001f) return;

            float carryWeight = Mathf.SmoothStep(0f, 1f, carryProgress);
            float aimWeight = Mathf.SmoothStep(0f, 1f, aimProgress);
            float totalWeight = Mathf.Max(carryWeight, aimWeight);

            if (carryWeight > 0.001f)
            {
                Vector3 readyDir = ComputeReadyCarryDirection(
                    chestForward,
                    readyCarryPitchDegrees,
                    _carryWalkPhase,
                    moveFactor * (1f - aimWeight),
                    carryWalkPitchAmplitude,
                    carryWalkYawAmplitude,
                    armPhaseOffset);
                Vector3 targetBarrel = Vector3.Slerp(readyDir, fireAimDir, aimWeight).normalized;
                float upperForward = Mathf.Lerp(bentElbowIdleForward, bentElbowFireForward, aimWeight);
                Vector3 targetUpper = PlayerArmRigMath.ComputeBentElbowUpperArmDirection(
                    targetBarrel,
                    chestForward,
                    sideSign,
                    upperForward,
                    bentElbowOutwardClearance);
                ApplyArmAimPose(upperArm, lowerArm, elbowMount, targetUpper, targetBarrel, totalWeight);
            }
            else
            {
                Vector3 targetUpper = (fireAimDir + Vector3.up * upperArmAimPitchBias).normalized;
                ApplyArmAimPose(upperArm, lowerArm, elbowMount, targetUpper, fireAimDir, aimWeight);
            }
        }

        private void ApplyArmAimPose(
            Transform upperArm,
            Transform lowerArm,
            Transform elbowMount,
            Vector3 targetUpperDir,
            Vector3 targetBarrelDir,
            float weight)
        {
            if (upperArm == null || lowerArm == null || elbowMount == null) return;

            Vector3 currentUpper = lowerArm.position - upperArm.position;
            if (currentUpper.sqrMagnitude > 1e-6f)
            {
                Quaternion upperDelta = Quaternion.FromToRotation(currentUpper.normalized, targetUpperDir);
                upperArm.rotation = Quaternion.Slerp(Quaternion.identity, upperDelta, weight) * upperArm.rotation;
            }

            Vector3 currentBarrel = elbowMount.forward;
            if (currentBarrel.sqrMagnitude > 1e-6f)
            {
                Quaternion lowerDelta = Quaternion.FromToRotation(currentBarrel.normalized, targetBarrelDir);
                lowerArm.rotation = Quaternion.Slerp(Quaternion.identity, lowerDelta, weight) * lowerArm.rotation;
            }
        }
    }
}
