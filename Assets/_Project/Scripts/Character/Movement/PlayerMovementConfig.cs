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

        [Header("Rotation")]
        [Min(0.1f)]
        public float turnSpeed = 14f;

        [Header("Grounding")]
        public float gravity = -20f;
    }
}
