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

        [Header("References")]
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private Animator animator;
        [SerializeField] private Transform visualRoot;

        [Header("Locomotion")]
        [SerializeField, Min(0.01f)] private float moveSpeedThreshold = 0.2f;
        [SerializeField, Min(0f)] private float blendDampTime = 0.08f;
        [SerializeField] private bool groundAnimatorLocalY = true;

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
        }

        private void Update()
        {
            if (motor == null || animator == null || !animator.isActiveAndEnabled)
            {
                return;
            }

            Vector3 velocity = motor.PlanarVelocity;
            float planarSpeed = velocity.magnitude;
            float referenceSpeed = motor.EffectiveMoveSpeed;
            Vector3 facingForward = visualRoot != null ? visualRoot.forward : transform.forward;

            Vector2 localMove = ComputeLocalMoveVector(velocity, facingForward, referenceSpeed, moveSpeedThreshold);
            float normalizedSpeed = ComputeNormalizedSpeed(planarSpeed, referenceSpeed, moveSpeedThreshold);
            bool isMoving = ShouldPlayRun(planarSpeed, moveSpeedThreshold);

            animator.SetBool(IsMovingHash, isMoving);
            animator.SetFloat(SpeedHash, normalizedSpeed, blendDampTime, Time.deltaTime);
            animator.SetFloat(MoveXHash, localMove.x, blendDampTime, Time.deltaTime);
            animator.SetFloat(MoveZHash, localMove.y, blendDampTime, Time.deltaTime);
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
            float scale = Mathf.Clamp(planarSpeed / Mathf.Max(0.1f, referenceSpeed), 0f, 1.5f);

            float moveX = Vector3.Dot(moveDir, right) * scale;
            float moveZ = Vector3.Dot(moveDir, forward) * scale;
            return new Vector2(moveX, moveZ);
        }
    }
}
