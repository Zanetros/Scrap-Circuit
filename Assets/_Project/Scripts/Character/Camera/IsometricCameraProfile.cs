using UnityEngine;

namespace ScrapCircuit.Character
{
    [CreateAssetMenu(
        fileName = "IsometricCameraProfile",
        menuName = "Scrap Circuit/Camera/Isometric Camera Profile")]
    public sealed class IsometricCameraProfile : ScriptableObject
    {
        [Header("Projection")]
        [Tooltip("True = true orthographic isometric. False = perspective with low FOV (3D depth with isometric feel).")]
        public bool useOrthographic = false;

        [Range(15f, 65f)]
        public float fieldOfView = 35f;

        [Min(2f)]
        public float orthographicSize = 8.5f;

        [Min(0.01f)]
        public float nearClipPlane = 0.1f;

        [Min(10f)]
        public float farClipPlane = 200f;

        [Header("Framing & Angles")]
        [Range(15f, 85f)]
        public float pitchAngle = 45f;

        [Range(-180f, 180f)]
        public float yawAngle = 45f;

        [Min(2f)]
        public float cameraDistance = 20f;

        public Vector3 targetOffset = new Vector3(0f, 0.5f, 0f);

        [Header("Follow Damping")]
        public Vector3 followDamping = new Vector3(0.35f, 0.35f, 0.35f);

        [Header("Lookahead")]
        public bool lookaheadEnabled = true;

        [Range(0f, 1f)]
        public float lookaheadTime = 0.15f;

        [Range(0f, 30f)]
        public float lookaheadSmoothing = 6f;
    }
}
