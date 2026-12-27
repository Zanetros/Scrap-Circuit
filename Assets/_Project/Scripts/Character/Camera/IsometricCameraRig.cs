using Unity.Cinemachine;
using UnityEngine;

namespace ScrapCircuit.Character
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CinemachineCamera))]
    [RequireComponent(typeof(CinemachinePositionComposer))]
    public sealed class IsometricCameraRig : MonoBehaviour
    {
        [Header("Modular Profile")]
        [SerializeField] private IsometricCameraProfile profile;

        [Header("Runtime Target")]
        [SerializeField] private Transform followTarget;

        [Header("Inline Overrides (used if Profile is null)")]
        [SerializeField] private bool useOrthographic = false;
        [SerializeField, Range(15f, 65f)] private float fieldOfView = 35f;
        [SerializeField, Min(2f)] private float orthographicSize = 8.5f;
        [SerializeField, Range(15f, 85f)] private float pitchAngle = 45f;
        [SerializeField, Range(-180f, 180f)] private float yawAngle = 45f;
        [SerializeField, Min(2f)] private float cameraDistance = 20f;
        [SerializeField] private Vector3 targetOffset = new Vector3(0f, 0.5f, 0f);
        [SerializeField] private Vector3 followDamping = new Vector3(0.35f, 0.35f, 0.35f);
        [SerializeField] private bool lookaheadEnabled = true;
        [SerializeField, Range(0f, 1f)] private float lookaheadTime = 0.15f;
        [SerializeField, Range(0f, 30f)] private float lookaheadSmoothing = 6f;

        private CinemachineCamera _cinemachineCamera;
        private CinemachinePositionComposer _positionComposer;

        public IsometricCameraProfile ActiveProfile => profile;
        public float ActiveYawAngle => profile != null ? profile.yawAngle : yawAngle;

        private void Awake()
        {
            CacheComponents();
            ApplySettings();
        }

        private void OnEnable()
        {
            CacheComponents();
            ApplySettings();
        }

        private void OnValidate()
        {
            CacheComponents();
            ApplySettings();
        }

        private void LateUpdate()
        {
            // Keep live inspector tweaks on the ScriptableObject profile reflected immediately.
            if (profile != null)
            {
                ApplySettings();
            }
        }

        public void SetProfile(IsometricCameraProfile newProfile)
        {
            profile = newProfile;
            ApplySettings();
        }

        public void SetFollowTarget(Transform target)
        {
            followTarget = target;
            if (_cinemachineCamera != null)
            {
                _cinemachineCamera.Follow = followTarget;
            }
        }

        public void ApplySettings()
        {
            if (_cinemachineCamera == null || _positionComposer == null)
            {
                return;
            }

            if (followTarget != null && _cinemachineCamera.Follow != followTarget)
            {
                _cinemachineCamera.Follow = followTarget;
            }

            bool ortho = profile != null ? profile.useOrthographic : useOrthographic;
            float fov = profile != null ? profile.fieldOfView : fieldOfView;
            float orthoSize = profile != null ? profile.orthographicSize : orthographicSize;
            float nearClip = profile != null ? profile.nearClipPlane : 0.1f;
            float farClip = profile != null ? profile.farClipPlane : 200f;
            float pitch = profile != null ? profile.pitchAngle : pitchAngle;
            float yaw = profile != null ? profile.yawAngle : yawAngle;
            float distance = profile != null ? profile.cameraDistance : cameraDistance;
            Vector3 offset = profile != null ? profile.targetOffset : targetOffset;
            Vector3 damping = profile != null ? profile.followDamping : followDamping;
            bool useLookahead = profile != null ? profile.lookaheadEnabled : lookaheadEnabled;
            float laTime = profile != null ? profile.lookaheadTime : lookaheadTime;
            float laSmooth = profile != null ? profile.lookaheadSmoothing : lookaheadSmoothing;

            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);

            LensSettings lens = _cinemachineCamera.Lens;
            lens.ModeOverride = ortho
                ? LensSettings.OverrideModes.Orthographic
                : LensSettings.OverrideModes.Perspective;
            lens.FieldOfView = fov;
            lens.OrthographicSize = orthoSize;
            lens.NearClipPlane = nearClip;
            lens.FarClipPlane = farClip;
            _cinemachineCamera.Lens = lens;

            _positionComposer.CameraDistance = distance;
            _positionComposer.TargetOffset = offset;
            _positionComposer.Damping = damping;

            LookaheadSettings lookahead = _positionComposer.Lookahead;
            lookahead.Enabled = useLookahead;
            lookahead.IgnoreY = true;
            lookahead.Time = laTime;
            lookahead.Smoothing = laSmooth;
            _positionComposer.Lookahead = lookahead;
        }

        public Vector3 InputToWorldDirection(Vector2 moveInput)
        {
            Quaternion yawRotation = Quaternion.Euler(0f, ActiveYawAngle, 0f);
            Vector3 forward = yawRotation * Vector3.forward;
            Vector3 right = yawRotation * Vector3.right;
            Vector3 worldDir = forward * moveInput.y + right * moveInput.x;
            return worldDir.sqrMagnitude > 1f ? worldDir.normalized : worldDir;
        }

        private void CacheComponents()
        {
            if (_cinemachineCamera == null)
            {
                _cinemachineCamera = GetComponent<CinemachineCamera>();
            }

            if (_positionComposer == null)
            {
                _positionComposer = GetComponent<CinemachinePositionComposer>();
            }
        }
    }
}
