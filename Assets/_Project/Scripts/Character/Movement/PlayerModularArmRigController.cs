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
        [SerializeField, Range(-0.35f, 0.35f)] private float upperArmAimPitchBias = -0.10f;

        private IAimProvider _aimProvider;
        private Transform _leftUpperArm;
        private Transform _leftLowerArm;
        private Transform _leftHand;
        private Transform _rightUpperArm;
        private Transform _rightLowerArm;
        private Transform _rightHand;
        private Transform _leftElbowMount;
        private Transform _rightElbowMount;
        private float _leftAimProgress;
        private float _rightAimProgress;
        private float _leftAimHoldTimer;
        private float _rightAimHoldTimer;
        private bool _isBound;
        private bool _isSubscribed;

        public Transform LeftElbowMount => _leftElbowMount;
        public Transform RightElbowMount => _rightElbowMount;
        public float LeftAimProgress => _leftAimProgress;
        public float RightAimProgress => _rightAimProgress;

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

            bool leftFiring = socketSystem.IsLeftChannelFiring && _leftElbowMount != null && _leftElbowMount.childCount > 0;
            bool rightFiring = socketSystem.IsRightChannelFiring && _rightElbowMount != null && _rightElbowMount.childCount > 0;

            _leftAimProgress = StepAimProgress(
                _leftAimProgress,
                leftFiring,
                ref _leftAimHoldTimer,
                dt,
                aimRaiseDuration,
                aimLowerDuration,
                aimHoldAfterFireSeconds);

            _rightAimProgress = StepAimProgress(
                _rightAimProgress,
                rightFiring,
                ref _rightAimHoldTimer,
                dt,
                aimRaiseDuration,
                aimLowerDuration,
                aimHoldAfterFireSeconds);

            SyncEquippedArmReadiness();

            if (_leftAimProgress <= 0.001f && _rightAimProgress <= 0.001f)
            {
                return;
            }

            Vector3 aimDir = ResolveFlatAimDirection();
            if (_leftAimProgress > 0.001f)
            {
                float leftWeight = Mathf.SmoothStep(0f, 1f, _leftAimProgress);
                ApplyArmAimPose(_leftUpperArm, _leftLowerArm, _leftElbowMount, aimDir, leftWeight);
            }

            if (_rightAimProgress > 0.001f)
            {
                float rightWeight = Mathf.SmoothStep(0f, 1f, _rightAimProgress);
                ApplyArmAimPose(_rightUpperArm, _rightLowerArm, _rightElbowMount, aimDir, rightWeight);
            }
        }

        public static float StepAimProgress(
            float currentProgress,
            bool isFiring,
            ref float holdTimer,
            float dt,
            float raiseDuration,
            float lowerDuration,
            float holdAfterFireSeconds)
        {
            float safeDt = Mathf.Max(0f, dt);
            if (isFiring)
            {
                holdTimer = Mathf.Max(0f, holdAfterFireSeconds);
            }
            else if (holdTimer > 0f)
            {
                holdTimer = Mathf.Max(0f, holdTimer - safeDt);
            }

            bool shouldHoldRaised = isFiring || holdTimer > 0f;
            float duration = shouldHoldRaised
                ? Mathf.Max(0.01f, raiseDuration)
                : Mathf.Max(0.01f, lowerDuration);
            float target = shouldHoldRaised ? 1f : 0f;
            return Mathf.MoveTowards(Mathf.Clamp01(currentProgress), target, safeDt / duration);
        }

        public static bool IsAimProgressReady(float progress, float threshold)
        {
            return progress >= Mathf.Clamp(threshold, 0.01f, 1f);
        }

        private void SubscribeSocketEvents()
        {
            if (_isSubscribed || socketSystem == null)
            {
                return;
            }

            socketSystem.ModuleEquipped += HandleModuleEquipped;
            _isSubscribed = true;
        }

        private void UnsubscribeSocketEvents()
        {
            if (!_isSubscribed || socketSystem == null)
            {
                return;
            }

            socketSystem.ModuleEquipped -= HandleModuleEquipped;
            _isSubscribed = false;
        }

        private void HandleModuleEquipped(int socketIndex, ModuleDefinition definition)
        {
            SyncEquippedArmReadiness();
        }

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

        public static Vector3 ComputeInverseLossyScale(Vector3 lossyScale)
        {
            float sx = Mathf.Abs(lossyScale.x) > 0.0001f ? 1f / lossyScale.x : 1f;
            float sy = Mathf.Abs(lossyScale.y) > 0.0001f ? 1f / lossyScale.y : 1f;
            float sz = Mathf.Abs(lossyScale.z) > 0.0001f ? 1f / lossyScale.z : 1f;
            return new Vector3(sx, sy, sz);
        }

        public static Vector3 ComputeMountLocalScale(Vector3 boneLossyScale, bool mirrorX)
        {
            Vector3 invScale = ComputeInverseLossyScale(boneLossyScale);
            return mirrorX ? new Vector3(-invScale.x, invScale.y, invScale.z) : invScale;
        }

        private void ResolveReferences()
        {
            if (socketSystem == null)
            {
                socketSystem = GetComponent<ChassisSocketSystem>();
            }

            if (_aimProvider == null)
            {
                _aimProvider = GetComponent<IAimProvider>();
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

        private Vector3 ResolveFlatAimDirection()
        {
            Vector3 dir = (_aimProvider != null && _aimProvider.HasValidAim)
                ? _aimProvider.AimDirection
                : (visualRoot != null ? visualRoot.forward : transform.forward);
            dir.y = 0f;
            return dir.sqrMagnitude > 0.0001f ? dir.normalized : transform.forward;
        }

        private void ApplyArmAimPose(
            Transform upperArm,
            Transform lowerArm,
            Transform elbowMount,
            Vector3 aimDir,
            float weight)
        {
            if (upperArm == null || lowerArm == null || elbowMount == null)
            {
                return;
            }

            Vector3 currentUpper = lowerArm.position - upperArm.position;
            if (currentUpper.sqrMagnitude > 1e-6f)
            {
                Vector3 targetUpper = (aimDir + Vector3.up * upperArmAimPitchBias).normalized;
                Quaternion upperDelta = Quaternion.FromToRotation(currentUpper.normalized, targetUpper);
                upperArm.rotation = Quaternion.Slerp(Quaternion.identity, upperDelta, weight) * upperArm.rotation;
            }

            Vector3 currentBarrel = elbowMount.forward;
            if (currentBarrel.sqrMagnitude > 1e-6f)
            {
                Quaternion lowerDelta = Quaternion.FromToRotation(currentBarrel.normalized, aimDir);
                lowerArm.rotation = Quaternion.Slerp(Quaternion.identity, lowerDelta, weight) * lowerArm.rotation;
            }
        }
    }
}
