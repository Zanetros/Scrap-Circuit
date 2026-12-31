using UnityEngine;

namespace ScrapCircuit.Enemies
{
    [CreateAssetMenu(
        fileName = "TorchEnemyConfig",
        menuName = "Scrap Circuit/Enemies/Torch Enemy Config")]
    public sealed class TorchEnemyConfig : ScriptableObject
    {
        [Header("Navigation")]
        [Min(0.5f)]
        public float moveSpeed = 4.6f;

        [Min(1f)]
        public float acceleration = 14f;

        [Min(30f)]
        public float angularSpeed = 360f;

        [Min(0.05f)]
        public float repathInterval = 0.15f;

        [Min(0.5f)]
        public float stoppingDistance = 2.4f;

        [Header("Torch Attack (Short Range)")]
        [Min(0.5f)]
        public float attackRange = 3.0f;

        [Min(0.5f)]
        public float attackExitRange = 3.8f;

        [Range(5f, 90f)]
        public float aimAngleTolerance = 35f;

        [Min(1f)]
        public float aimTurnSpeed = 10f;

        [Min(0f)]
        public float windupDuration = 0.35f;

        [Min(0.1f)]
        public float burstDuration = 1.25f;

        [Min(0.1f)]
        public float cooldownDuration = 0.85f;

        [Header("Torch Damage")]
        [Min(0f)]
        public float damagePerSecond = 20f;

        [Min(0.05f)]
        public float damageTickInterval = 0.2f;

        [Range(5f, 90f)]
        public float flameConeHalfAngle = 32f;

        [Header("Hit Stun")]
        [Min(0f)]
        public float hitStunDuration = EnemyHitStunTracker.DefaultDuration;
    }
}
