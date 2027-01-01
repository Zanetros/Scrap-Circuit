using UnityEngine;

namespace ScrapCircuit.Character
{
    public static class PlayerArmRigMath
    {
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

        public static Vector3 ComputeReadyCarryDirection(
            Vector3 flatAimDir,
            float pitchDegrees,
            float walkPhase,
            float moveFactor,
            float pitchAmplitude,
            float yawAmplitude,
            float armPhaseOffset)
        {
            Vector3 aim = new Vector3(flatAimDir.x, 0f, flatAimDir.z);
            aim = aim.sqrMagnitude > 0.0001f ? aim.normalized : Vector3.forward;
            Vector3 rightAxis = Vector3.Cross(Vector3.up, aim);
            rightAxis = rightAxis.sqrMagnitude > 0.0001f ? rightAxis.normalized : Vector3.right;

            float move = Mathf.Clamp01(moveFactor);
            float dynamicPitch = pitchDegrees + Mathf.Sin(walkPhase * 2f) * pitchAmplitude * move;
            float dynamicYaw = Mathf.Sin(walkPhase + armPhaseOffset) * yawAmplitude * move;
            Quaternion offset = Quaternion.AngleAxis(dynamicYaw, Vector3.up) * Quaternion.AngleAxis(-dynamicPitch, rightAxis);
            return (offset * aim).normalized;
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

        public static Vector3 ComputeChestForward(Vector3 leftShoulderPos, Vector3 rightShoulderPos, Vector3 fallbackForward)
        {
            Vector3 shoulderRight = rightShoulderPos - leftShoulderPos;
            shoulderRight.y = 0f;
            if (shoulderRight.sqrMagnitude > 0.0001f)
            {
                Vector3 forward = Vector3.Cross(shoulderRight.normalized, Vector3.up);
                if (forward.sqrMagnitude > 0.0001f)
                {
                    return forward.normalized;
                }
            }

            Vector3 fallback = new Vector3(fallbackForward.x, 0f, fallbackForward.z);
            return fallback.sqrMagnitude > 0.0001f ? fallback.normalized : Vector3.forward;
        }

        public static Vector3 ClampFlatDirectionToCone(Vector3 targetDir, Vector3 referenceForward, float maxAngleDegrees)
        {
            Vector3 refFlat = new Vector3(referenceForward.x, 0f, referenceForward.z);
            refFlat = refFlat.sqrMagnitude > 0.0001f ? refFlat.normalized : Vector3.forward;

            Vector3 targetFlat = new Vector3(targetDir.x, 0f, targetDir.z);
            if (targetFlat.sqrMagnitude <= 0.0001f)
            {
                return refFlat;
            }

            targetFlat.Normalize();
            float limit = Mathf.Clamp(maxAngleDegrees, 0f, 180f);
            float signedAngle = Vector3.SignedAngle(refFlat, targetFlat, Vector3.up);
            if (Mathf.Abs(signedAngle) <= limit)
            {
                return targetFlat;
            }

            float clamped = Mathf.Clamp(signedAngle, -limit, limit);
            return (Quaternion.AngleAxis(clamped, Vector3.up) * refFlat).normalized;
        }

        public static Vector3 ComputeBentElbowUpperArmDirection(
            Vector3 barrelDir,
            Vector3 chestForward,
            float sideSign,
            float forwardBlend,
            float outwardBlend)
        {
            Vector3 fwd = new Vector3(barrelDir.x, 0f, barrelDir.z);
            if (fwd.sqrMagnitude <= 0.0001f)
            {
                fwd = new Vector3(chestForward.x, 0f, chestForward.z);
            }
            fwd = fwd.sqrMagnitude > 0.0001f ? fwd.normalized : Vector3.forward;

            Vector3 chest = new Vector3(chestForward.x, 0f, chestForward.z);
            chest = chest.sqrMagnitude > 0.0001f ? chest.normalized : fwd;

            Vector3 chestRight = Vector3.Cross(Vector3.up, chest);
            chestRight = chestRight.sqrMagnitude > 0.0001f ? chestRight.normalized : Vector3.right;

            Vector3 dir = Vector3.down + fwd * forwardBlend + chestRight * (sideSign * outwardBlend);
            return dir.normalized;
        }
    }
}
