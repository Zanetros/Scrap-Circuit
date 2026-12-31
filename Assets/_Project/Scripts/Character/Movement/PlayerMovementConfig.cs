using UnityEngine;

namespace ScrapCircuit.Character
{
    [CreateAssetMenu(
        fileName = "PlayerMovementConfig",
        menuName = "Scrap Circuit/Character/Player Movement Config")]
    public sealed class PlayerMovementConfig : ScriptableObject
    {
        [Header("Planar Movement")]
        [Min(0.1f)]
        public float moveSpeed = 7.5f;

        [Min(0.1f)]
        public float acceleration = 45f;

        [Min(0.1f)]
        public float deceleration = 55f;

        [Tooltip("Move speed multiplier applied while actively firing (0.5 = half speed).")]
        [Range(0f, 1f)]
        public float firingMoveSpeedMultiplier = 0.5f;

        [Header("Rotation")]
        [Min(0.1f)]
        public float turnSpeed = 18f;

        [Header("Grounding")]
        public float gravity = -20f;

        [Header("Dash")]
        [Min(1f)]
        public float dashSpeed = 20f;

        [Range(0.05f, 0.5f)]
        public float dashDuration = 0.16f;

        [Min(0.05f)]
        public float dashCooldown = 0.75f;

        [Range(0f, 0.25f)]
        public float dashInputBufferTime = 0.12f;

        [Tooltip("If true, dashes in the current move input direction when moving, or aim direction when stationary.")]
        public bool dashTowardMoveInput = true;

        [Header("Mass & Inertia Scaling")]
        [Min(1f)]
        public float baseMass = 10f;

        [Tooltip("Higher values slow top speed more as attached mass increases.")]
        [Range(0f, 1.5f)]
        public float massSpeedPenaltyExponent = 0.35f;

        [Tooltip("Floor for top speed multiplier so heavy builds never feel completely stuck.")]
        [Range(0.15f, 1f)]
        public float minSpeedMultiplier = 0.45f;

        [Tooltip("Higher values increase acceleration/deceleration inertia (heavier drift) as mass increases.")]
        [Range(0f, 1.5f)]
        public float massInertiaExponent = 0.65f;

        [Tooltip("Higher values shorten dash speed/distance as mass increases.")]
        [Range(0f, 1.5f)]
        public float massDashSpeedExponent = 0.30f;

        [Tooltip("Higher values increase dash cooldown slightly as mass increases.")]
        [Range(0f, 1.5f)]
        public float massDashCooldownExponent = 0.25f;
    }
}
