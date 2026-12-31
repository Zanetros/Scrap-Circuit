using UnityEngine;

namespace ScrapCircuit.Character
{
    public static class PlayerTurnInPlaceMath
    {
        public static void UpdateState(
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
            float dt = Mathf.Max(0f, deltaTime);
            float delta = Mathf.DeltaAngle(currentBodyYaw, targetAimYaw);
            float absDelta = Mathf.Abs(delta);

            if (isMoving)
            {
                float t = 1f - Mathf.Exp(-Mathf.Max(0.1f, movingAlignSpeed) * dt);
                float step = delta * t;
                newBodyYaw = Mathf.Repeat(currentBodyYaw + step, 360f);
                isTurning = false;
                yawVelocityDegPerSec = dt > 0.0001f ? step / dt : 0f;
                return;
            }

            float safeStop = Mathf.Max(0.5f, stopAngle);
            float safeStart = Mathf.Max(safeStop + 1f, startAngle);
            bool turning = wasTurning ? absDelta > safeStop : absDelta >= safeStart;

            if (!turning)
            {
                newBodyYaw = Mathf.Repeat(currentBodyYaw, 360f);
                isTurning = false;
                yawVelocityDegPerSec = 0f;
                return;
            }

            float safeMinSpeed = Mathf.Max(10f, minTurnSpeedDegPerSec);
            float safeMaxSpeed = Mathf.Max(safeMinSpeed, maxTurnSpeedDegPerSec);
            float desiredSpeed = Mathf.Clamp(absDelta * Mathf.Max(0.5f, catchupRate), safeMinSpeed, safeMaxSpeed);
            float maxStep = desiredSpeed * dt;
            float signedStep = Mathf.Sign(delta) * Mathf.Min(absDelta, maxStep);

            newBodyYaw = Mathf.Repeat(currentBodyYaw + signedStep, 360f);
            float remaining = Mathf.Abs(Mathf.DeltaAngle(newBodyYaw, targetAimYaw));
            isTurning = remaining > safeStop;
            yawVelocityDegPerSec = dt > 0.0001f ? signedStep / dt : 0f;
        }

        public static float ComputeBlend(float yawVelocityDegPerSec, float referenceTurnSpeedDegPerSec)
        {
            if (Mathf.Abs(yawVelocityDegPerSec) < 1f)
            {
                return 0f;
            }

            float refSpeed = Mathf.Max(10f, referenceTurnSpeedDegPerSec);
            return Mathf.Clamp(yawVelocityDegPerSec / refSpeed, -1f, 1f);
        }

        public static Vector2 ComputeFallbackMoveVector(
            float yawVelocityDegPerSec,
            float referenceTurnSpeedDegPerSec,
            float maxStepWeight)
        {
            float absVel = Mathf.Abs(yawVelocityDegPerSec);
            if (absVel < 1f)
            {
                return Vector2.zero;
            }

            float refSpeed = Mathf.Max(10f, referenceTurnSpeedDegPerSec);
            float weight = Mathf.Clamp01(absVel / refSpeed) * Mathf.Clamp01(maxStepWeight);
            float sign = Mathf.Sign(yawVelocityDegPerSec);
            return new Vector2(sign * weight, -0.15f * weight);
        }

        public static float ComputePlaybackSpeed(
            float yawVelocityDegPerSec,
            float referenceTurnSpeedDegPerSec,
            float minAnimSpeed,
            float maxAnimSpeed)
        {
            float absVel = Mathf.Abs(yawVelocityDegPerSec);
            if (absVel < 1f)
            {
                return 1f;
            }

            float refSpeed = Mathf.Max(10f, referenceTurnSpeedDegPerSec);
            float safeMin = Mathf.Max(0.1f, minAnimSpeed);
            float safeMax = Mathf.Max(safeMin, maxAnimSpeed);
            return Mathf.Clamp(absVel / refSpeed, safeMin, safeMax);
        }

        public static float ComputeUpperBodyAimTwist(float bodyYaw, float aimYaw, float maxTwistDegrees)
        {
            float delta = Mathf.DeltaAngle(bodyYaw, aimYaw);
            float limit = Mathf.Max(0f, maxTwistDegrees);
            return Mathf.Clamp(delta, -limit, limit);
        }
    }
}
