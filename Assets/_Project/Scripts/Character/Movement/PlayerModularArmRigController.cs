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
        [SerializeField] private bool rollRightArm180 = true;

        [Header("Firing Arm Aim")]
        [SerializeField, Min(1f)] private float aimRaiseSpeed = 24f;
        [SerializeField, Min(1f)] private float aimLowerSpeed = 10f;
        [SerializeField, Min(0f)] private float aimHoldAfterFireSeconds = 0.18f;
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
        private float _leftAimWeight;
        private float _rightAimWeight;
        private float _leftAimHoldTimer;
        private float _rightAimHoldTimer;
        private bool _isBound;

        public Transform LeftElbowMount => _leftElbowMount;
        public Transform RightElbowMount => _rightElbowMount;

        private void Awake()
        {
            ResolveReferences();
        }

        private void Start()
        {
            BindBoneSocketsIfNeeded();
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

            _leftAimWeight = StepAimWeight(_leftAimWeight, leftFiring, ref _leftAimHoldTimer, dt);
            _rightAimWeight = StepAimWeight(_rightAimWeight, rightFiring, ref _rightAimHoldTimer, dt);

            if (_leftAimWeight <= 0.002f && _rightAimWeight <= 0.002f)
            {
                return;
            }

            Vector3 aimDir = ResolveFlatAimDirection();
            if (_leftAimWeight > 0.002f)
            {
                ApplyArmAimPose(_leftUpperArm, _leftLowerArm, _leftElbowMount, aimDir, _leftAimWeight);
            }

            if (_rightAimWeight > 0.002f)
            {
                ApplyArmAimPose(_rightUpperArm, _rightLowerArm, _rightElbowMount, aimDir, _rightAimWeight);
            }
        }

        private float StepAimWeight(float currentWeight, bool isFiring, ref float holdTimer, float dt)
        {
            if (isFiring)
            {
                holdTimer = aimHoldAfterFireSeconds;
            }
            else if (holdTimer > 0f)
            {
                holdTimer = Mathf.Max(0f, holdTimer - dt);
            }

            bool shouldHoldRaised = isFiring || holdTimer > 0f;
            float speed = shouldHoldRaised ? aimRaiseSpeed : aimLowerSpeed;
            float smooth = 1f - Mathf.Exp(-speed * dt);
            return Mathf.Lerp(currentWeight, shouldHoldRaised ? 1f : 0f, smooth);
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
                _leftElbowMount = EnsureElbowMount(_leftLowerArm, _leftHand, "ElbowMount_Left", 0f);
                socketSystem.SetSocketTransformOverride(ChassisSocketType.LeftArm, _leftElbowMount);
            }

            if (_rightLowerArm != null)
            {
                float roll = rollRightArm180 ? 180f : 0f;
                _rightElbowMount = EnsureElbowMount(_rightLowerArm, _rightHand, "ElbowMount_Right", roll);
                socketSystem.SetSocketTransformOverride(ChassisSocketType.RightArm, _rightElbowMount);
            }

            _isBound = _leftElbowMount != null || _rightElbowMount != null;
        }

        public static Vector3 ComputeInverseLossyScale(Vector3 lossyScale)
        {
            float sx = Mathf.Abs(lossyScale.x) > 0.0001f ? 1f / lossyScale.x : 1f;
            float sy = Mathf.Abs(lossyScale.y) > 0.0001f ? 1f / lossyScale.y : 1f;
            float sz = Mathf.Abs(lossyScale.z) > 0.0001f ? 1f / lossyScale.z : 1f;
            return new Vector3(sx, sy, sz);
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

        private Transform EnsureElbowMount(Transform lowerArmBone, Transform handBone, string mountName, float rollDegrees)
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
            mount.localScale = invScale;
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
